"""Refine the current skeletal sources, preserving anatomy, weights and weakpoints."""
import bpy, math, sys, json
from pathlib import Path
from mathutils import Euler, Quaternion, Vector
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model

root=Path(sys.argv[sys.argv.index('--')+1]);report={}
selected=sys.argv[sys.argv.index('--')+2:]
bugs=['Scavenger','Warrior','Charger','Hunter','BileSpewer','Titan','HiveGuard','BroodCommander','Stalker','Shrieker','PheromoneCaller']
robots=['Trooper','Berserker','Devastator','ScoutStrider','Hulk','RocketTrooper','RocketDevastator','AnnihilatorTank','Gunship']

def smooth(t): t=max(0,min(1,t));return t*t*(3-2*t)
def envelope(t,start,peak,end): return smooth((t-start)/(peak-start))*(1-smooth((t-peak)/(end-peak)))
def rotate(rig,name,angles):
    pb=rig.pose.bones.get(name)
    if pb is None:return
    delta=Euler(tuple(math.radians(a) for a in (-angles[0],-angles[2],-angles[1])),'XYZ').to_quaternion()
    basis=pb.bone.matrix_local.to_quaternion();pb.rotation_quaternion=basis.inverted()@delta@basis
def point(v):return (v.x,v.z,v.y)

for kind in bugs+robots:
    if selected and kind not in selected:continue
    organic=kind in bugs;vehicle=kind in ['AnnihilatorTank','Gunship']
    path=root/('Art/Scavenger/Scavenger_Skeletal.blend' if kind=='Scavenger' else f'Art/Enemies/{kind}/{kind}_Skeletal.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path))
    rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    rest={b.name:(list(b.head_local),list(b.tail_local),b.parent.name if b.parent else None) for b in rig.data.bones}
    rig.animation_data_clear()
    for pb in rig.pose.bones:pb.rotation_mode='QUATERNION';pb.rotation_quaternion=Quaternion();pb.location=(0,0,0);pb.scale=(1,1,1)
    bpy.context.view_layer.update()
    added=0
    if kind in ['Warrior','Hunter','HiveGuard','BroodCommander','Trooper','Berserker','RocketTrooper']:
        collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
        for obj in list(collection.objects):
            if obj.get('forest_motion_detail'):bpy.data.objects.remove(obj,do_unlink=True)
        parts=[o for o in collection.objects if o.type=='MESH']
        m=Model.__new__(Model);m.name=kind;m.mat=parts[0].data.materials[0];m.source=collection;m.parts=[];m.rig=rig
        for bone in rig.data.bones:
            if not bone.name.startswith('Leg.') or not bone.name.endswith('.Lower'):continue
            knee=Vector(point(bone.head_local));side=-1 if '.L.' in bone.name else 1
            length=(bone.tail_local-bone.head_local).length;r=max(.022,min(.095,length*.10))
            # A small protective joint collar attaches exactly to the articulated
            # knee. It moves with that lower limb and uses the existing atlas.
            a=knee+Vector((side*r*.25,0,0));b=knee+Vector((side*r*.85,0,0))
            m.tube('Articulated knee collar',[a,b],[r,r*.88],bone.name,'ochre' if organic else 'steel',12)
        if not organic:
            for suffix in ['L','R']:
                name='Arm.'+suffix
                if name not in rig.data.bones:continue
                b=rig.data.bones[name];start=Vector(point(b.head_local));end=Vector(point(b.tail_local))
                side=-1 if suffix=='L' else 1
                m.tube('Recessed shoulder actuator cable',[start+Vector((side*.025,-.02,-.075)),
                    start.lerp(end,.4)+Vector((side*.04,0,-.085)),start.lerp(end,.72)+Vector((0,.02,-.06))],
                    [.018,.018,.014],name,'rubber',8)
            head=Vector(point(rig.data.bones['Head Joint'].head_local));cy=1.19;width=.62;depth=.33
            # Keep the original head/torso envelope and articulation. Faceted
            # overlapping panels replace the featureless rectangular front.
            for side in [-1,1]:
                vertices=[(side*.015,cy+.23,.206),(side*.263,cy+.18,.174),
                    (side*.22,cy-.20,.236),(side*.015,cy-.16,.265)]
                vertices+= [(x,y,z-.025) for x,y,z in vertices]
                m.mesh('Sloped split chest armour',vertices,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'Chest','armor')
                m.box('Recessed cheek guard',head+Vector((side*.135,-.066,.155)),(.062,.108,.052),'Head Joint','armor',.012)
                m.tube('Angular helmet side rim',[head+Vector((side*.17,-.02,-.075)),
                    head+Vector((side*.175,.09,-.04)),head+Vector((side*.14,.13,.115))],
                    [.026,.026,.018],'Head Joint','armor',10)
                m.box('Recessed chest fastener',(side*.21,cy+.12,.209),(.025,.025,.012),'Chest','steel',.005)
                knee=Vector(point(rig.data.bones['Leg.'+('L' if side<0 else 'R')+'.0.Lower'].head_local))
                m.box('Knee front protective cap',knee+Vector((0,.035,.085)),(.12,.11,.055),
                    'Leg.'+('L' if side<0 else 'R')+'.0.Lower','armor',.018)
            m.box('Sloped helmet brow',head+Vector((0,.095,.145)),(.28,.053,.08),'Head Joint','armor',.012)
            m.box('Central sternum connector',(0,cy-.015,.275),(.035,.19,.018),'Chest','steel',.006)
            for i in range(3):
                m.box('Rear heat exchanger slot',((i-1)*.105,cy,-.305),(.048,.28,.025),'Chest','optic',.005)
            if kind=='Trooper':
                elbow=Vector(point(rig.data.bones['Forearm.R'].head_local))
                m.box('Integrated rifle heat shield',elbow+Vector((0,-.065,.63)),(.105,.09,.25),'Forearm.R','armor',.012)
                for i in range(3):
                    m.box('Rifle heat shield vent',elbow+Vector((.057,-.065,.56+i*.06)),(.008,.038,.023),'Forearm.R','rubber',.002)
                m.tube('Reinforced rifle muzzle sleeve',[elbow+Vector((0,-.07,.88)),elbow+Vector((0,-.07,.97))],
                    [.047,.042],'Forearm.R','steel',12)
        for obj in m.parts:
            obj['forest_motion_detail']=True;obj.parent=rig
            mod=obj.modifiers.new('Weighted skeleton','ARMATURE');mod.object=rig
        parts.extend(m.parts);added=len(m.parts)
        for obj in list(bpy.data.objects):
            if obj.type=='MESH' and obj.name in [kind+'_LOD0',kind+'_LOD1']:bpy.data.objects.remove(obj,do_unlink=True)
        for p in parts:p.hide_set(False)
        near=m.join_export(kind+'_LOD0',parts);far=m.join_export(kind+'_LOD1',parts,.30)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in [near,far,rig]:obj.hide_set(False);obj.select_set(True)
        bpy.context.view_layer.objects.active=rig
        bpy.ops.export_scene.fbx(filepath=str(root/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),use_selection=True,
            object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
        for obj in [near,far]:obj.hide_render=True;obj.hide_set(True)
    heavy=kind in ['Charger','Titan','Hulk','AnnihilatorTank'];agile=kind in ['Hunter','Stalker','Shrieker']
    shooter=not organic and kind!='Berserker';spewer=kind in ['BileSpewer','Titan']
    amplitude=.6 if heavy else 1.15 if agile else 1
    actions={}
    for label,duration in [('Idle',2.),('Walk',1.),('Attack',.8),('Call',2.3)]:
        old=bpy.data.actions.get(label)
        if old:bpy.data.actions.remove(old)
        rig.animation_data_create();rig.animation_data.action=None;frames=round(duration*30)
        for frame in range(frames+1):
            t=frame/frames;phase=t*math.tau;bpy.context.scene.frame_set(frame+1)
            for pb in rig.pose.bones:pb.rotation_quaternion=Quaternion()
            walk=label=='Walk';idle=label=='Idle';attack=label=='Attack'
            wind=envelope(t,0,.38,.64) if attack else 0
            strike=envelope(t,.43,.64,1) if attack else 0
            recover=envelope(t,.68,.79,1) if attack else 0
            call=envelope(t,0,.22,1) if label=='Call' else 0
            wave=math.sin(phase);double=math.sin(phase*2)
            if organic:
                rotate(rig,'Thorax',((double*1.8*amplitude if walk else wave*.55)-wind*(12 if heavy else 7)+strike*(15 if not spewer else -5)-call*8,
                    wave*2*amplitude if walk else 0,wave*(.7 if heavy else 1.5) if walk else 0))
                rotate(rig,'Abdomen' if kind=='Scavenger' else 'Abdomen.01',
                    ((double*1.1 if walk else wave*.7)+wind*4-strike*5+call*5,wave*1.6*amplitude if walk else 0,0))
                rotate(rig,'Abdomen.02',((math.sin(phase-.4)*1.6 if walk else wave*.7)+wind*3-strike*3,wave*2.2*amplitude if walk else 0,0))
            else:
                rotate(rig,'Pelvis',(1.5 if walk else 0,wave*3.5*amplitude if walk else 0,wave*1.4*amplitude if walk else 0))
                rotate(rig,'Spine',(2.5 if walk else 0,-wave*2.4*amplitude if walk else 0,0))
                rotate(rig,'Chest',(-wind*(4 if shooter else 10)+strike*(5 if shooter else 14)+recover*2,
                    -wave*2.7*amplitude if walk else wave*1.6,0))
            scan=wave*(5 if not organic else 9) if idle else wave*2.3*amplitude if walk else 0
            rotate(rig,'Head Joint',(-wind*(4 if shooter else 14)+strike*(3 if shooter else 18)-call*20,scan,0))
            rotate(rig,'Turret Joint',(-wind*2+strike*3,wave*11 if idle else wave*2 if walk else 0,0))
            for side,suffix in [(-1,'L'),(1,'R')]:
                opposite=math.sin(phase+(math.pi if side<0 else 0))
                # Robot gun arms remain braced; free arms counter the hips.
                swing=(3 if shooter and side>0 else 11)*amplitude*opposite if walk else 0
                slash=strike*(1 if side<0 else .82)
                rotate(rig,'Arm.'+suffix,(swing-wind*(12 if shooter else 35)+slash*(4 if shooter else 46)
                    -(96*call if side>0 and not organic else 0),side*(wind*8-slash*(2 if shooter else 14)),side*(-wind*7+slash*9)))
                rotate(rig,'Forearm.'+suffix,(-wind*(8 if shooter else 20)+slash*(3 if shooter else 16)
                    -(26*call if side>0 and not organic else 0),0,0))
                rotate(rig,'Jaw.'+suffix,(-wind*5,side*(wind*26-strike*17+wave*(1.2 if idle else 0)),0))
                for name,lag in [('Antenna.'+suffix,0),('Antenna.'+suffix+'.Base',0),('Antenna.'+suffix+'.Tip',.45)]:
                    rotate(rig,name,(math.sin(phase+side-lag)*(3.5 if idle else 5)-call*11,side*wave*2.5,0))
                rotate(rig,'Wing.'+suffix,(0,0,side*math.sin(phase*(4 if kind=='Shrieker' else 1))*(27 if kind=='Shrieker' else 2.2)))
            for pb in rig.pose.bones:
                if pb.name!='Root' and not pb.name.startswith('Leg.'):
                    pb.keyframe_insert('rotation_quaternion',frame=frame+1,group=pb.name)
        action=rig.animation_data.action;action.name=label;action.use_fake_user=True;actions[label]=action
        bpy.context.scene.frame_start=1;bpy.context.scene.frame_end=frames+1
        folder=root/f'Assets/Animations/Enemies/Source/{kind}';folder.mkdir(parents=True,exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig
        bpy.ops.export_scene.fbx(filepath=str(folder/(label+'.fbx')),use_selection=True,object_types={'ARMATURE'},
            axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,
            bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
    assert rest=={b.name:(list(b.head_local),list(b.tail_local),b.parent.name if b.parent else None) for b in rig.data.bones}
    rig.animation_data.action=actions['Idle'];bpy.context.scene.frame_set(1)
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(path))
    report[kind]={'bones_preserved':len(rest),'actions':4,'impact_phase':.64,'added_joint_parts':added,'profile':'heavy' if heavy else 'agile' if agile else 'ranged_braced' if shooter else 'organic' if organic else 'melee'}
    print('ENEMY_PERFORMANCE_READY '+kind,flush=True)
manifest=root/'Art/ForestMotionPolish/EnemyActions.asset.json'
if selected and manifest.exists():
    prior=json.loads(manifest.read_text(encoding='utf8'));prior.update(report);report=prior
manifest.write_text(json.dumps(report,indent=2),encoding='utf8')
