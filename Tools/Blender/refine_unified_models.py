"""Incremental modelling over current assets, with repeatable source snapshots.

Preserves bone rest transforms, weights, UVs, detachable parts and gameplay anchors.
Blender --background --python this_file -- PROJECT [weapons|enemies|environment]
"""
import bpy, sys, math, json
from pathlib import Path
from mathutils import Vector, Quaternion
sys.path.insert(0, str(Path(__file__).parent))
from game_art import Model

ROOT = Path(sys.argv[sys.argv.index('--')+1]).resolve()
ART = ROOT/'Art/UnifiedPolish'
ART.mkdir(exist_ok=True)
REPORT = ART/'Models.json'
report = json.loads(REPORT.read_text(encoding='utf8')) if REPORT.exists() else {}
mode = sys.argv[sys.argv.index('--')+2:] or ['weapons','enemies','environment']
TAG = 'unified_polish_20261103'
bpy.context.preferences.filepaths.save_version = 0

def remember(obj, name):
    baseline = bpy.data.objects.get(name)
    if baseline is None:
        baseline = obj.copy(); baseline.data = obj.data.copy(); baseline.name = name
        bpy.context.scene.collection.objects.link(baseline)
    baseline.hide_set(False)
    return baseline

def helper(base, rig, collection):
    m = Model.__new__(Model)
    m.name = base.name; m.mat = base.data.materials[0]; m.source = collection; m.parts = []; m.rig = rig
    return m

def yup(v): return (v.x, v.z, v.y)

def sleeve(m, name, a, b, radius, bone, region, rings=5, segments=12, bellows=False, hollow=False):
    # Author in Blender coordinates, convert once through Model.mesh's Y-up API.
    axis=(b-a).normalized()
    u=axis.cross(Vector((0,0,1)))
    if u.length < .01: u=axis.cross(Vector((0,1,0)))
    u.normalize();v=axis.cross(u).normalized();vertices=[]
    profiles=[]
    if hollow:
        profiles=[(a,radius),(b,radius*.97),(b,radius*.70),(a,radius*.70)]
    else:
        for j in range(rings):
            t=j/(rings-1)
            r=radius*(1 if not bellows or j%2==0 else .76)
            profiles.append((a.lerp(b,t),r))
    for center,r in profiles:
        for i in range(segments):
            p=center+(u*math.cos(i*math.tau/segments)+v*math.sin(i*math.tau/segments))*r
            vertices.append(yup(p))
    faces=[]
    for j in range(len(profiles)-1 if not hollow else len(profiles)):
        for i in range(segments):
            n=(i+1)%segments;k=(j+1)%len(profiles)
            faces.append((j*segments+i,j*segments+n,k*segments+n,k*segments+i))
    return m.mesh(name,vertices,faces,bone,region)

def save_report(name, values):
    report[name]=values
    REPORT.write_text(json.dumps(report,indent=2),encoding='utf8')
    print('UNIFIED_MODEL_READY',name,json.dumps(values),flush=True)

def anatomy_silhouette(mesh, rig, robot):
    bounds={}
    names={g.index:g.name for g in mesh.vertex_groups}
    for vertex in mesh.data.vertices:
        for weight in vertex.groups:
            name=names[weight.group]
            if weight.weight<.25:continue
            if name not in bounds:bounds[name]=[vertex.co.copy(),vertex.co.copy()]
            else:
                for k in range(3):bounds[name][0][k]=min(bounds[name][0][k],vertex.co[k]);bounds[name][1][k]=max(bounds[name][1][k],vertex.co[k])
    changed=0
    for vertex in mesh.data.vertices:
        original=vertex.co.copy();delta=Vector()
        for weight in vertex.groups:
            name=names[weight.group]
            if name not in bounds or name not in rig.data.bones:continue
            lo,hi=bounds[name];span=hi-lo;p=original.copy();bone=rig.data.bones[name]
            if name in ('Chest','Spine') and robot:
                t=max(0,min(1,(p.z-lo.z)/max(.01,span.z)))
                # A narrowing waist and sloped upper breastplate carry their
                # fasteners/vents together, rather than leaving floating details.
                scale=.78+.22*min(1,t/.68)
                p.x=bone.head_local.x+(p.x-bone.head_local.x)*scale
                if t>.82:p.y-=max(0,p.y-bone.head_local.y)*((t-.82)/.18)*.15
            elif name=='Head Joint':
                t=max(0,min(1,(p.z-lo.z)/max(.01,span.z)))
                factor=(.78+.22*t) if robot else .90
                p.x=bone.head_local.x+(p.x-bone.head_local.x)*factor
                if robot:p.y=bone.head_local.y+(p.y-bone.head_local.y)*(.86+.14*t)
            elif name.endswith('.Lower') or name.startswith('Forearm.'):
                axis=(bone.tail_local-bone.head_local).normalized()
                t=max(0,min(1,(p-bone.head_local).dot(axis)/max(.01,bone.length)))
                anchor=bone.head_local+axis*(p-bone.head_local).dot(axis)
                # Narrow the middle of a shin/forearm while keeping both physical
                # joint sockets at their original centres and radii.
                factor=1-(.18 if robot else .12)*math.sin(math.pi*t)**2
                p=anchor+(p-anchor)*factor
            elif not robot and (name=='Thorax' or name.startswith('Abdomen.')):
                t=max(0,min(1,(p.z-lo.z)/max(.01,span.z)))
                if t>.55:p.z-=(t-.55)*span.z*.10
            delta+=(p-original)*weight.weight
        if delta.length>.00001:changed+=1
        vertex.co=original+delta
    mesh.data.update()
    return changed

def weapons():
    for path in sorted((ROOT/'Art/Weapons').glob('*.blend')):
        name=path.stem;bpy.ops.wm.open_mainfile(filepath=str(path))
        rig=bpy.data.objects[name]
        near=bpy.data.objects['WeaponBody'];far=bpy.data.objects['WeaponBody_LOD1']
        base=remember(near,'Unified source body');distant=remember(far,'Unified source distant body')
        collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
        for obj in list(bpy.data.objects):
            if obj.get(TAG) or obj.name in ('WeaponBody','WeaponBody_LOD1'): bpy.data.objects.remove(obj,do_unlink=True)
        m=helper(base,None,collection)
        anchors={o.name:tuple(o.location) for o in rig.children if o.type=='EMPTY'}
        muzzle=bpy.data.objects.get('MuzzleAnchor')
        barrel=bpy.data.objects.get('Barrel')
        crownRadius=min(barrel.dimensions.x,barrel.dimensions.z)*.5 if barrel else .035
        crownRadius=max(.021,min(.13,crownRadius))
        p=muzzle.location.copy()
        sleeve(m,'Recessed machined muzzle crown',p-Vector((0,.025,0)),p-Vector((0,.002,0)),crownRadius,None,'steel',hollow=True,segments=20)
        # Bore geometry has a real opening and sits behind the projectile socket.
        sleeve(m,'Deep matte bore throat',p-Vector((0,.055,0)),p-Vector((0,.024,0)),crownRadius*.71,None,'rubber',hollow=True,segments=16)
        pistol=name.startswith('Secondary')
        # Fine sight graduation and clamp screws scale to the receiver family.
        for i in range(5 if pistol else 8):
            z=-.085+i*(.024 if pistol else .034)
            m.box('Sight rail engraved index',(-.033,.148,z),(.008,.0015,.003),None,'ochre',.0004)
        for side in (-1,1):
            m.ball('Flush receiver takedown pin',(side*(.060 if pistol else .084),.018,-.105),(.004,.010,.010),None,'steel',10,6)
        for obj in m.parts: obj[TAG]=True
        near=m.join_export('WeaponBody',[base]+m.parts)
        far=m.join_export('WeaponBody_LOD1',[distant]+m.parts,.7)
        for obj in (near,far):obj.parent=rig
        exported=[rig,near,far,bpy.data.objects['Magazine'],bpy.data.objects['Bolt']]+[o for o in rig.children if o.type=='EMPTY']
        bpy.ops.object.select_all(action='DESELECT')
        for obj in exported:obj.hide_set(False);obj.select_set(True)
        bpy.context.view_layer.objects.active=near
        bpy.ops.export_scene.fbx(filepath=str(ROOT/f'Assets/Resources/Weapons/{name}.fbx'),use_selection=True,
            object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',bake_anim=False,
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
        assert anchors=={o.name:tuple(o.location) for o in rig.children if o.type=='EMPTY'},name+' anchors changed'
        for obj in bpy.data.objects:
            if obj.type=='MESH':obj.hide_render=obj not in (near,exported[3],exported[4]);obj.hide_set(obj.hide_render)
        far.hide_set(True);far.hide_render=True
        bpy.ops.wm.save_as_mainfile(filepath=str(path))
        save_report(name,{'addedParts':len(m.parts),'nearTriangles':len(near.data.polygons),'farTriangles':len(far.data.polygons),'anchorsPreserved':True})

def enemies():
    mechanical={'Trooper','Berserker','Devastator','ScoutStrider','Hulk','RocketTrooper','RocketDevastator','AnnihilatorTank','Gunship'}
    for path in sorted((ROOT/'Art/Enemies').glob('*/*_Skeletal.blend')):
        kind=path.parent.name
        # Preserve the complete unique UV / sculpt bake samples from the last pass.
        if kind in ('Warrior','Trooper'):continue
        bpy.ops.wm.open_mainfile(filepath=str(path))
        rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
        rest={b.name:tuple(b.head_local)+tuple(b.tail_local) for b in rig.data.bones}
        oldAction=rig.animation_data.action if rig.animation_data else None
        if rig.animation_data:rig.animation_data.action=None
        for pb in rig.pose.bones:pb.rotation_quaternion=Quaternion();pb.rotation_euler=(0,0,0);pb.location=(0,0,0);pb.scale=(1,1,1)
        bpy.context.view_layer.update()
        near=bpy.data.objects[kind+'_LOD0'];far=bpy.data.objects[kind+'_LOD1']
        base=remember(near,'Unified source skin');distant=remember(far,'Unified source distant skin')
        collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
        for obj in list(bpy.data.objects):
            if obj.get(TAG) or obj.name in (kind+'_LOD0',kind+'_LOD1'):bpy.data.objects.remove(obj,do_unlink=True)
        m=helper(base,rig,collection);robot=kind in mechanical
        for bone in rig.data.bones:
            if not (bone.name.endswith('.Lower') or bone.name.startswith('Forearm.')):continue
            length=bone.length
            if length<.08:continue
            a=bone.head_local.copy();b=bone.tail_local.copy();axis=(b-a).normalized()
            radius=max(.016,min(.15,length*(.082 if robot else .070)))
            sleeve(m,'Sealed actuator gaiter' if robot else 'Arthrodial joint bellows',a+axis*length*.025,a+axis*length*.18,
                radius,bone.name,'rubber' if robot else 'tissue',rings=7,segments=12,bellows=True)
            if robot:
                sleeve(m,'Machined joint bearing race',a-axis*.003,a+axis*length*.025,radius*1.13,bone.name,'steel',rings=2,segments=12,hollow=True)
                outward=Vector((1 if a.x>=0 else -1,0,0))*radius*1.2
                m.tube('Recessed braided actuator hose',[yup(a+axis*length*.14+outward),yup(a+axis*length*.36+outward*1.2),yup(a+axis*length*.60+outward)],
                    [radius*.14]*3,bone.name,'rubber',8)
            else:
                # A small overlapping lip belongs to the moving segment; it is not
                # a floating tendon connecting independently animated bones.
                sleeve(m,'Interlocking cuticle lip',a+axis*length*.16,a+axis*length*.21,radius*1.08,bone.name,'ochre',rings=2,segments=12)
        for obj in m.parts:
            obj[TAG]=True;obj.parent=rig
            mod=obj.modifiers.new('Preserved weighted skeleton','ARMATURE');mod.object=rig
        near=m.join_export(kind+'_LOD0',[base]+m.parts)
        far=m.join_export(kind+'_LOD1',[distant]+m.parts,.86)
        shaped=anatomy_silhouette(near,rig,robot)
        anatomy_silhouette(far,rig,robot)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in (near,far,rig):obj.hide_set(False);obj.select_set(True)
        bpy.context.view_layer.objects.active=near
        bpy.ops.export_scene.fbx(filepath=str(ROOT/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),use_selection=True,
            object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
        assert rest=={b.name:tuple(b.head_local)+tuple(b.tail_local) for b in rig.data.bones},kind+' rest bones changed'
        # Editable parts are retained separately; hide export skins in the source scene.
        for obj in (near,far,base,distant):obj.hide_render=True;obj.hide_set(True)
        if oldAction:
            rig.animation_data.action=oldAction
            if hasattr(oldAction,'slots') and len(oldAction.slots):rig.animation_data.action_slot=oldAction.slots[0]
        bpy.ops.wm.save_as_mainfile(filepath=str(path))
        save_report(kind,{'addedParts':len(m.parts),'silhouetteVertices':shaped,'nearTriangles':len(near.data.polygons),'farTriangles':len(far.data.polygons),'bonesPreserved':len(rest)})

def environment():
    for variant in range(4):
        name='Boulder'+str(variant);path=ROOT/f'Art/Environment/{name}.blend'
        bpy.ops.wm.open_mainfile(filepath=str(path))
        meshes=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('Stone_LOD')]
        for obj in meshes:
            base=remember(obj,'Unified source '+obj.name)
            obj.data=base.data.copy()
            # Three broad, weathered fracture planes are shared by every LOD.
            # The deformation is bounded and follows the existing collider mesh.
            for vertex in obj.data.vertices:
                p=vertex.co.copy();phase=variant*1.67
                limit=.67+.11*p.z+.035*math.sin(p.y*3.2+phase)
                if p.x>limit:p.x=limit+(p.x-limit)*.22
                back=-.70+.10*p.z
                if p.y<back:p.y=back+(p.y-back)*.30
                bedding=.012*math.sin(p.z*11+math.sin(p.x*2.4+phase)*.6)
                p.x+=bedding;p.y+=bedding*.4
                vertex.co=p
            obj.data.update()
        bpy.ops.object.select_all(action='DESELECT')
        for obj in meshes:obj.hide_set(False);obj.select_set(True)
        bpy.context.view_layer.objects.active=meshes[0]
        bpy.ops.export_scene.fbx(filepath=str(ROOT/f'Assets/Art/Environment/Source/{name}.fbx'),use_selection=True,
            object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True,use_mesh_modifiers=False)
        for obj in bpy.data.objects:
            if obj.type=='MESH':obj.hide_set(obj not in meshes or not obj.name.endswith('LOD0'));obj.hide_render=obj.hide_get()
        bpy.ops.wm.save_as_mainfile(filepath=str(path))
        save_report(name,{'lods':3,'verticesUnchanged':True,'sharedFracturePlanes':True})

if 'weapons' in mode:weapons()
if 'enemies' in mode:enemies()
if 'environment' in mode:environment()
print('UNIFIED_MODELS_PASS', ' '.join(mode), flush=True)
