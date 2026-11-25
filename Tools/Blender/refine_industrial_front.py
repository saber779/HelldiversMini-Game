"""Blender: rebuild the nine Terminid close skins and Automaton landmark close meshes.
Run: blender -b --python-exit-code 1 --python Tools/Blender/refine_industrial_front.py -- <project>
Source FBX rig, rest transforms, distant mesh and material atlas UVs are retained.
"""
import bpy
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from game_art import Model, material

ROOT = Path(sys.argv[sys.argv.index('--')+1]).resolve() if '--' in sys.argv else Path.cwd()
ART = ROOT/'Art/IndustrialFront'
CUTICLE = ROOT/'Assets/Resources/Enemies/Roster/Surfaces/FieldCuticle'
BUGS = ('Charger', 'Hunter', 'BileSpewer', 'Titan', 'HiveGuard', 'BroodCommander', 'Stalker', 'Shrieker', 'PheromoneCaller')
PROPS = ('IndustrialFactory', 'CargoContainer', 'TrenchWall', 'RadarMast', 'PipeManifold', 'TankWreck', 'RuinedTower')


def open_source(path):
    bpy.ops.wm.open_mainfile(filepath=str(path))
    bpy.context.preferences.filepaths.save_version = 0


def export(path, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.hide_set(False); obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'ARMATURE','MESH'},
        axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False,
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS')


def bounds(obj):
    return [tuple(float(fn(v.co[i] for v in obj.data.vertices)) for i in (0,2,1)) for fn in (min,max)]


def add_bug_detail(name, model, rig):
    def tube(label, pts, radius, bone, zone='tissue'):
        assert bone in rig.data.bones, bone
        model.tube(label, pts, radius, bone, zone, 8)

    def shell(label, centre, w, length, rise, bone, zone='armor'):
        assert bone in rig.data.bones, bone
        return model.plate(label, centre, w, length, rise, bone, zone)

    def head_parts(prefix):
        return sorted((o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith(prefix)), key=lambda o:o.name)

    for side, s in ((-1,'L'),(1,'R')):
        x,z,y = rig.data.bones['Jaw.'+s].head_local.xzy
        scale = abs(x)/.17
        for j in range(3):
            q = (x-side*j*.021*scale,z-j*.012*scale,y+(.052+j*.055)*scale)
            tube('Inset mandibular tooth', [q,(q[0]-side*.023*scale,q[1]+.01*scale,q[2]+.019*scale),
                (q[0]-side*.052*scale,q[1]-.013*scale,q[2]+.032*scale)], [.018*scale,.011*scale,.002], 'Jaw.'+s, 'ochre')

        if name in ('Hunter','Stalker','Shrieker'):
            wing = next(o for o in head_parts('Swept wing membrane') if o.vertex_groups[0].name == 'Wing.'+s)
            # Put veins on the real membrane plane, following the same wing joint.
            a,b,c,d = [tuple(v.co.xzy) for v in wing.data.vertices[:4]]
            def mix(p,q,t): return tuple(j+(k-j)*t for j,k in zip(p,q))
            for i,t in enumerate((.24,.41,.61,.81)):
                p = mix(a,d,t*.7); q = mix(b,c,t); mid = mix(p,q,.54)
                pts = [(v[0],v[1]+.004,v[2]) for v in (p,mid,q)]
                tube('Wing membrane branch '+str(i),pts,[.013,.011,.004],'Wing.'+s,
                     {'Hunter':'ochre','Stalker':'armor','Shrieker':'tissue'}[name])
            if name == 'Shrieker':
                for t in (.24,.49,.70):
                    p=mix(b,c,t)
                    tube('Flight membrane trailing hook',[p,(p[0]+side*.035,p[1]-.008,p[2]-.067),
                        (p[0]+side*.052,p[1]-.022,p[2]-.11)],[.021,.013,.003],'Wing.'+s,'ochre')
            elif name == 'Stalker':
                p = mix(a,b,.37)
                tube('Swept elytral ridge',[a,p,mix(b,c,.12)],[.033,.025,.006],'Wing.'+s,'armor')
            else:
                p=(side*.31,.805,.21)
                tube('Hooked shoulder spur',[p,(side*.40,.86,.12),(side*.51,.825,.02)],[.045,.029,.005],'Thorax','ochre')

        elif name in ('BileSpewer','PheromoneCaller'):
            # Place folds against the existing reservoir envelope, not over the attack opening.
            sacs = [o for o in bpy.data.objects if o.type=='MESH' and ('reservoir' in o.name.lower() or 'pheromone gland' in o.name.lower())]
            for obj in sacs:
                lo,hi=bounds(obj); cx,cy,cz=[(a+b)*.5 for a,b in zip(lo,hi)]
                if cx*side < -.01 or (name=='BileSpewer' and abs(cx)>.03): continue
                width=(hi[0]-lo[0])*.5; height=(hi[1]-lo[1])*.5; length=(hi[2]-lo[2])*.5
                if width < .065: continue
                bone=obj.vertex_groups[0].name
                for j,t in enumerate((-.36,.10,.43) if name=='BileSpewer' else (0,)):
                    steps=[]
                    for a in (-.67,-.35,-.10,.26,.53):
                        e=math.sqrt(1-a*a-t*t); steps.append((cx+side*width*e,cy+height*a,cz+length*(t+.05*a)))
                    r=min(.027,width*.12)
                    tube('Reservoir branching seam',steps,[r*.45,r,r,r*.7,r*.32],bone,'green' if name=='BileSpewer' else 'ochre')
            if name == 'PheromoneCaller':
                for i in range(3):
                    p=(side*.28,1.12,-.08-i*.28)
                    tube('Flared pheromone spiracle',[p,(side*.38,1.26,p[2]-.045),(side*.40,1.33,p[2]-.085)],
                         [.064,.047,.061],'Thorax' if i==0 else 'Abdomen.01','armor')
                    q=(side*.401,1.331,p[2]-.085)
                    tube('Spiracle dark opening',[q,(q[0]+side*.009,q[1]+.009,q[2]-.007)],[.035,.032],
                         'Thorax' if i==0 else 'Abdomen.01','rubber')

        elif name in ('HiveGuard','BroodCommander'):
            y = .69 if name=='HiveGuard' else .99
            for i in range(3):
                part=shell('Stacked forearm scale' if name=='HiveGuard' else 'Serrated forearm flange',
                    (side*(.81+i*.047),y-i*.036,.96+i*.119),.122-i*.019,.265,.067,'Forearm.'+s,
                    'armor' if name=='HiveGuard' else 'tissue')
                for v in part.data.vertices: v.co.z -= (side*v.co.x-(.81+i*.047))*.48
            if name=='BroodCommander':
                for i in range(3):
                    p=(side*(.24+i*.052),1.21-i*.024,.70-i*.13)
                    tube('Brood crown spur',[p,(p[0]+side*.046,p[1]+.112,p[2]-.064),
                        (p[0]+side*.089,p[1]+.15,p[2]-.14)],[.065,.043,.004],'Head Joint','ochre')

        elif name=='Charger':
            for i in range(3):
                shell('Overlapped impact shield lamina',(side*(.27+i*.07),1.22-i*.044,1.20-i*.112),
                      .16,.48,.141,'Head Joint','armor')
            for i in range(3):
                z=1.51-i*.11
                tube('Chipped edge of impact shield',[(side*.20,1.25,z),(side*.30,1.288,z-.048),
                    (side*.39,1.23,z-.088)],[.013,.016,.005],'Head Joint','ochre')

        elif name=='Titan':
            for i in range(4):
                z=.27-i*.37; bone=('Thorax','Abdomen.01','Abdomen.01','Abdomen.02')[i]
                part=shell('Ventral rib surrounding bile gland',(side*(.62+.02*i),3.36,z),.20,.57,.15,bone,'armor')
                for v in part.data.vertices: v.co.z += (side*v.co.x-.65)*.84
                tube('Ventral gland flexure',[(side*.12,2.875,z+.15),(side*.40,2.894,z+.047),
                    (side*.61,3.05,z-.025)],[.025,.039,.019],'Thorax','green')


def bug(name):
    open_source(ROOT/f'Art/Enemies/{name}/{name}_Skeletal.blend')
    rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    near,far=(bpy.data.objects[f'{name}_LOD{i}'] for i in range(2))
    before=len(near.data.polygons)
    action=rig.animation_data.action if rig.animation_data else None
    if rig.animation_data: rig.animation_data.action=None
    for bone in rig.pose.bones: bone.matrix_basis.identity()
    bpy.context.view_layer.update()
    mat=material([bpy.data.images.load(str(CUTICLE/(tex+'.png'))) for tex in ('BaseColor','Normal','MetallicSmoothness')]); mat.name='FieldCuticle'
    model=Model(name+' close field details',mat); model.rig=rig
    add_bug_detail(name,model,rig)
    for obj in model.parts:
        obj.parent=rig; obj.data.uv_layers[0].name=near.data.uv_layers[0].name
    near.hide_set(False); near.name=name+'_BaseNear'
    polished=model.join_export(name+'_LOD0',[near]+model.parts); polished.parent=rig
    assert len(polished.data.materials)==2 and all(v.groups for v in polished.data.vertices)
    assert len(polished.data.polygons)-before < 4400
    export(ROOT/f'Assets/Resources/Enemies/Roster/{name}/{name}.fbx',[rig,polished,far])
    if rig.animation_data: rig.animation_data.action=action
    for obj in [near,far]+model.parts: obj.hide_set(True); obj.hide_render=True
    for collection in bpy.data.collections:
        if collection.name.startswith('01 - Editable'):
            collection.hide_render=True
    polished.hide_render=False
    bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(ART/(name+'.blend')))
    return [before,len(polished.data.polygons),len(far.data.polygons)]


def add_prop_detail(name,m,b):
    def box(label,p,size,zone='steel',bevel=.025): m.box(label,p,size,None,zone,bevel)
    def tube(label,p,r,zone='steel'): m.tube(label,p,r,None,zone,10)
    x0,y0,z0=b[0]; x1,y1,z1=b[1]
    if name=='IndustrialFactory':
        # Loading door panels and side flues, kept clear of the gameplay exit.
        for side in (-1,1):
            sx=side*5.90
            for j in range(5):
                box('Recessed loading façade louver',(sx,3+j*.29,5.30),(1.65,.14,.16),'rubber')
            tube('Insulated side riser',[(side*6.96,1.02,-3.9),(side*7.31,1.45,-3.9),
                (side*7.31,5.92,-3.9),(side*6.92,6.40,-3.9)],[.14,.14,.14,.12],'steel')
            for y in (1.64,3.75,5.48):
                tube('Riser clamped coupling',[(side*7.31,y,-3.9),(side*7.31,y+.14,-3.9)],[.20,.20],'armor')
            for j in range(5):
                box('Bolt-on facade hazard strip',(side*(2.55+j*.185),.76,5.47),(.115,.11,.035),'ochre',.005)
    elif name=='CargoContainer':
        for z in (-.75,.75):
            for y in (.34,1.38,2.36):
                box('Stamped hinge plate',(2.94,y,z),(.13,.18,.24),'rubber')
            box('Oxidized latch handle',(3.02,1.13,z),(.14,.055,.32),'ochre')
        for side in (-1,1):
            box('Recessed freight identification plate',(-1.93,1.77,side*1.32),(.93,.34,.033),'rubber')
            for j in range(4): box('Raised freight stencil',(-2.20+j*.125,1.78,side*1.345),(.054,.13,.019),'ochre',.003)
    elif name=='TrenchWall':
        for x in (-1.61,1.61):
            s=math.copysign(1,x)
            for j in range(8):
                z=-1.95+j*.55
                box('Tieback bracket',(x,.34,z),(.14,.48,.10),'steel')
                tube('Drain coupling',[(x-s*.10,.21,z),(x+s*.035,.21,z)],[.077,.077],'rubber')
    elif name=='RadarMast':
        for j in range(13):
            y=1+j*.47
            box('Riveted maintenance ladder rung',(.00,y,-.67),(.46,.05,.055),'steel',.008)
        for x in (-.23,.23): box('Maintenance ladder rail',(x,3.8,-.66),(.046,5.88,.085),'steel')
        tube('External coaxial bundle',[(.61,.37,.54),(.68,2.1,.49),(.62,5.48,.42),(.31,7.3,.36)],[.075,.068,.057,.046],'rubber')
    elif name=='PipeManifold':
        for x in (-1.55,0,1.55):
            for z in (-.52,.52):
                box('Bolted manifold support shoe',(x,.13,z),(.53,.24,.46),'rubber')
                for a in (-.16,.16):
                    box('Manifold anchor nut',(x+a,.255,z),(.075,.064,.075),'steel')
        for x in (-1.39,1.41):
            tube('External pressure bypass',[(x,.27,-.71),(x,.68,-.85),(x,.91,-.69),(x,.91,-.36)],
                [.060,.058,.057,.057],'ochre')
    elif name=='TankWreck':
        for s in (-1,1):
            for i in range(9):
                box('Ripped outer track retaining cleat',(s*(max(abs(x0),abs(x1))-.13),.35,z0+.40+i*(z1-z0-.8)/8),(.14,.16,.11),'steel')
            tube('Fallen hydraulic line',[(s*.68,1.3,.78),(s*.89,.99,.96),(s*1.02,.91,1.44),(s*1.27,.73,1.57)],[.052,.049,.037,.026],'rubber')
    else:
        for x,y,z in [(-2,5.92,-1.7),(2,8.91,-1.7),(-2,8.10,1.8),(2,11.4,1.8)]:
            for i in range(3):
                u=x+(i-1)*.105
                tube('Bent reinforcing rod',[(u,y-.29,z),(u,y+.09,z),(u+.14,y+.38+i*.10,z+.18)],
                     [.022,.020,.018],'steel')
        for i in range(7):
            box('Remnant access ladder rung',(-1.98,6.1+i*.38,-2.08),(.64,.051,.064),'steel')


def prop(name):
    group='Landmarks' if name=='IndustrialFactory' else 'Battlefield'
    open_source(ROOT/f'Art/Environment/{group}/{name}.blend')
    near,*others=(bpy.data.objects[f'{name}_LOD{i}'] for i in range(3))
    before=len(near.data.polygons)
    m=Model(name+' engineering details',near.data.materials[0]); add_prop_detail(name,m,bounds(near))
    near.hide_set(False); near.name=name+'_BaseNear'
    close=m.join_export(name+'_LOD0',[near]+m.parts)
    assert len(close.data.materials)==1
    export(ROOT/f'Assets/Art/{group}/Source/{name}.fbx',[close]+others)
    for obj in [near,*others]+m.parts: obj.hide_set(True); obj.hide_render=True
    for collection in bpy.data.collections:
        if collection.name.startswith('01 - Editable'): collection.hide_render=True
    close.hide_render=False
    bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(ART/(name+'.blend')))
    return [before,len(close.data.polygons),*(len(o.data.polygons) for o in others)]


ART.mkdir(parents=True,exist_ok=True)
report={}
for name in (*BUGS,*PROPS):
    report[name]=bug(name) if name in BUGS else prop(name)
    print('INDUSTRIAL_FRONT_ASSET',name,report[name],flush=True)
(ART/'MeshCounts.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
