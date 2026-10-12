"""Extend existing editable models; export segmented skins and real keyed actions.

Original .blend files stay intact. Run Blender --background --python this_file -- project [kind ...].
Runtime leg contact remains distance-driven IK; the actions own the articulated upper body.
"""
import sys, math, json
from pathlib import Path
import bpy
from mathutils import Vector, Euler, Quaternion
sys.path.insert(0, str(Path(__file__).parent))
from game_art import Model, point
from refine_enemy_details import refine_parts, bake_surfaces

project = Path(sys.argv[sys.argv.index('--') + 1])
selected = sys.argv[sys.argv.index('--') + 2:]
bugs = ['Scavenger', 'Warrior', 'Charger', 'Hunter', 'BileSpewer', 'Titan', 'HiveGuard',
        'BroodCommander', 'Stalker', 'Shrieker', 'PheromoneCaller']
robots = ['Trooper', 'Berserker', 'Devastator', 'ScoutStrider', 'Hulk', 'RocketTrooper',
          'RocketDevastator', 'AnnihilatorTank', 'Gunship']
durations = {'Idle': 2.0, 'Walk': 1.0, 'Attack': .8, 'Call': 2.3}
manifest_path = project / 'Art/Enemies/SkeletalAnimations.asset.json'
manifest = json.loads(manifest_path.read_text(encoding='utf8')) if manifest_path.exists() else {}
bake_surfaces(project/'Assets/Resources/Enemies/Roster/Surfaces')

def smooth(t):
    t = min(1, max(0, t)); return t*t*(3-2*t)

def add_bone(rig, name, head, parent):
    if name in rig.data.edit_bones: return
    bone = rig.data.edit_bones.new(name)
    bone.head = point(head); bone.tail = point((head[0], head[1]+.15, head[2]))
    bone.parent = rig.data.edit_bones[parent]

def rigid(obj, name):
    obj.vertex_groups.clear()
    group = obj.vertex_groups.new(name=name)
    group.add(list(range(len(obj.data.vertices))), 1.0, 'REPLACE')

def blend(obj, centers, axis):
    obj.vertex_groups.clear()
    groups = {name: obj.vertex_groups.new(name=name) for name,_ in centers}
    centers = sorted(centers, key=lambda item: item[1])
    for vertex in obj.data.vertices:
        value = vertex.co[axis]
        if value <= centers[0][1]: weights = [(centers[0][0], 1.0)]
        elif value >= centers[-1][1]: weights = [(centers[-1][0], 1.0)]
        else:
            for (left,a),(right,b) in zip(centers, centers[1:]):
                if a <= value <= b:
                    t = smooth((value-a)/(b-a)); weights = [(left,1-t),(right,t)]; break
        for name, weight in weights:
            if weight > .00001: groups[name].add([vertex.index], weight, 'REPLACE')

def rotate(rig, name, angles):
    pb = rig.pose.bones.get(name)
    if pb is None: return
    # Convert model X/Y/Z into the exported bone's original local basis.
    delta = Euler(tuple(math.radians(a) for a in (-angles[0],-angles[2],-angles[1])), 'XYZ').to_quaternion()
    basis = pb.bone.matrix_local.to_quaternion()
    pb.rotation_quaternion = basis.inverted() @ delta @ basis

for kind in [name for name in bugs+robots if not selected or name in selected]:
    organic = kind in bugs
    vehicle = kind in ['AnnihilatorTank', 'Gunship']
    source = project / ('Art/Scavenger/Scavenger.blend' if kind == 'Scavenger' else f'Art/Enemies/{kind}/{kind}.blend')
    bpy.ops.wm.open_mainfile(filepath=str(source))
    rig = next(obj for obj in bpy.data.objects if obj.type == 'ARMATURE')
    collection = next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    parts = [obj for obj in collection.objects if obj.type == 'MESH']
    if not parts: raise RuntimeError('Missing editable anatomy: '+kind)
    rig.animation_data_clear()
    for pb in rig.pose.bones:
        pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = Quaternion(); pb.location = (0,0,0); pb.scale = (1,1,1)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.select_all(action='DESELECT'); rig.hide_set(False); rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    head = rig.data.edit_bones.get('Head Joint')
    if organic and kind != 'Scavenger':
        centers = [(name, sum(v.co.y for v in obj.data.vertices)/len(obj.data.vertices)) for name,obj in
                   [(obj.name,obj) for obj in parts] if 'abdomen' in name.lower() or 'reservoir' in name.lower()]
        center_z = centers[0][1] if centers else -.25
        cy = head.head.z - .08
        front = min(head.head.y*.5, .5)
        add_bone(rig, 'Thorax', (0,cy,front), 'Root')
        add_bone(rig, 'Abdomen.01', (0,cy,center_z-.12), 'Thorax')
        add_bone(rig, 'Abdomen.02', (0,cy,center_z-.62), 'Abdomen.01')
        head.parent = rig.data.edit_bones['Thorax']
        for bone in rig.data.edit_bones:
            if bone.name.startswith(('Arm.','Wing.')) and bone.parent.name == 'Root': bone.parent = rig.data.edit_bones['Thorax']
            if bone.name.startswith('Leg.') and bone.name.endswith('.Upper'):
                parent = 'Thorax' if bone.head.y > center_z+.15 else 'Abdomen.01' if bone.head.y > center_z-.4 else 'Abdomen.02'
                bone.parent = rig.data.edit_bones[parent]
    elif not organic and not vehicle:
        hips = [bone.head.z for bone in rig.data.edit_bones if bone.name.startswith('Leg.') and bone.name.endswith('.Upper')]
        pelvis_y = sum(hips)/len(hips)
        chest_y = head.head.z-.28
        add_bone(rig, 'Pelvis', (0,pelvis_y,-.03), 'Root')
        add_bone(rig, 'Spine', (0,(pelvis_y+chest_y)*.5,0), 'Pelvis')
        add_bone(rig, 'Chest', (0,chest_y,0), 'Spine')
        head.parent = rig.data.edit_bones['Chest']
        for bone in rig.data.edit_bones:
            if bone.name.startswith('Arm.') and bone.parent.name == 'Root': bone.parent = rig.data.edit_bones['Chest']
            if bone.name.startswith('Leg.') and bone.name.endswith('.Upper'): bone.parent = rig.data.edit_bones['Pelvis']
    elif vehicle:
        turret = rig.data.edit_bones['Turret Joint']
        add_bone(rig, 'Barrel Recoil', (0,turret.head.z,turret.head.y+.45), 'Turret Joint')
        if kind == 'AnnihilatorTank':
            for side,suffix in [(-1,'L'),(1,'R')]:
                for index in range(7): add_bone(rig, f'Wheel.{suffix}.{index}', (side*1.6,.34,-1.35+index*.45), 'Root')
    bpy.ops.object.mode_set(mode='OBJECT')
    mixed = 0
    if organic and kind != 'Scavenger':
        centers = [(name,rig.data.bones[name].head_local.y) for name in ['Thorax','Abdomen.01','Abdomen.02']]
        for obj in parts:
            if [group.name for group in obj.vertex_groups] != ['Root']: continue
            name = obj.name.lower()
            if any(word in name for word in ['soft','reservoir','vein','gland','weakpoint','swollen']):
                blend(obj, centers, 1); mixed += len(obj.data.vertices)
            else:
                z = sum(v.co.y for v in obj.data.vertices)/len(obj.data.vertices)
                rigid(obj, min(centers, key=lambda item:abs(z-item[1]))[0])
    elif not organic and not vehicle:
        centers = [(name,rig.data.bones[name].head_local.z) for name in ['Pelvis','Spine','Chest']]
        for obj in parts:
            if [group.name for group in obj.vertex_groups] != ['Root']: continue
            if 'Spine piston' in obj.name:
                blend(obj, centers, 2); mixed += len(obj.data.vertices)
            else: rigid(obj, 'Pelvis' if 'Hip armour' in obj.name else 'Chest')
    elif vehicle:
        wheel_index = {-1:0, 1:0}
        for obj in parts:
            if any(text in obj.name for text in ['Long cannon','Cannon reinforcement sleeve','Underwing cannon']): rigid(obj,'Barrel Recoil')
            if kind == 'AnnihilatorTank' and obj.name.startswith('Road wheel'):
                side = -1 if sum(v.co.x for v in obj.data.vertices) < 0 else 1
                rigid(obj, f'Wheel.{"L" if side<0 else "R"}.{wheel_index[side]}'); wheel_index[side] += 1

    detail_stats = refine_parts(kind, organic, rig, collection, parts)
    actions = {}
    scene = bpy.context.scene; scene.render.fps = 30
    for label,duration in durations.items():
        rig.animation_data_create(); rig.animation_data.action = None
        frames = round(duration*30)
        for frame in range(frames+1):
            scene.frame_set(frame+1)
            for pb in rig.pose.bones: pb.rotation_quaternion = Quaternion(); pb.location = (0,0,0)
            t = frame/frames; cycle = t*math.tau
            wind = smooth(t/.40)*(1-smooth((t-.40)/.24)) if label == 'Attack' else 0
            strike = smooth((t-.46)/.18)*(1-smooth((t-.64)/.36)) if label == 'Attack' else 0
            calling = smooth(t/.22)*(1-smooth((t-.78)/.22)) if label == 'Call' else 0
            walk = label == 'Walk'
            bob = math.sin(cycle); sway = math.sin(cycle*2)
            heavy = kind in ['Charger','Titan','Hulk','AnnihilatorTank']
            agile = kind in ['Hunter','Stalker','Shrieker']
            shooter = not organic and kind != 'Berserker'
            weight = .65 if heavy else 1.12 if agile else 1
            wind *= 1.20 if heavy else 1
            strike *= .82 if heavy else 1.12 if agile else 1
            if organic:
                rotate(rig,'Thorax', ((2.6*weight if walk else .6)*sway-wind*7+strike*11-calling*9, bob*2 if walk else 0,bob*1.4 if walk else 0))
                rotate(rig,'Abdomen' if kind=='Scavenger' else 'Abdomen.01', (sway*1.5+wind*4-strike*5,bob*2 if walk else 0,0))
                rotate(rig,'Abdomen.02', (sway*1.8+wind*3-strike*3,bob*3 if walk else 0,0))
            else:
                rotate(rig,'Pelvis', (1 if walk else 0,bob*4 if walk else 0,bob*1.5 if walk else 0))
                rotate(rig,'Spine', (2 if walk else 0,-bob*3 if walk else 0,0))
                rotate(rig,'Chest', (wind*-6+strike*10,-bob*3 if walk else bob*1.5,0))
            rotate(rig,'Head Joint', (-wind*(5 if shooter else 18)+strike*(4 if shooter else 16)-calling*22,bob*(3 if walk else 8),0))
            rotate(rig,'Turret Joint', (-wind*3+strike*2,bob*12 if label=='Idle' else 0,0))
            for side,suffix in [(-1,'L'),(1,'R')]:
                sign = math.sin(cycle+(math.pi if side<0 else 0))
                arm_x = sign*(4 if shooter and side>0 else 12)*weight if walk else \
                    -wind*(18 if shooter else 40)+strike*(5 if shooter else 52)
                rotate(rig,'Arm.'+suffix, (arm_x-(95*calling if side>0 and not organic else 0),
                    side*(wind*11-strike*(4 if shooter else 16)),side*(-wind*8+strike*10)))
                rotate(rig,'Forearm.'+suffix, (-wind*(12 if shooter else 23)+strike*(3 if shooter else 18)
                    -(25*calling if side>0 and not organic else 0),0,0))
                rotate(rig,'Jaw.'+suffix, (-wind*6,side*(wind*25-strike*14+math.sin(cycle)*1.3),0))
                rotate(rig,'Antenna.'+suffix, (math.sin(cycle+side)*4-calling*10,side*bob*3,0))
                rotate(rig,'Antenna.'+suffix+'.Base', (math.sin(cycle+side)*4-calling*10,side*bob*3,0))
                rotate(rig,'Antenna.'+suffix+'.Tip', (math.sin(cycle+side*.5)*5,0,0))
                flap = 27 if kind=='Shrieker' else 2.5 if kind=='Gunship' else 2
                rotate(rig,'Wing.'+suffix, (0,0,side*math.sin(cycle*(4 if kind=='Shrieker' else 1))*flap))
            for pb in rig.pose.bones:
                if pb.name != 'Root' and not pb.name.startswith('Leg.'):
                    pb.keyframe_insert('rotation_quaternion',frame=frame+1,group=pb.name)
        action = rig.animation_data.action; action.name = label; action.use_fake_user = True
        actions[label] = action
        rig.animation_data.action = action; scene.frame_start = 1; scene.frame_end = frames+1
        animation_folder = project / f'Assets/Animations/Enemies/Source/{kind}'
        animation_folder.mkdir(parents=True,exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active = rig
        bpy.ops.export_scene.fbx(filepath=str(animation_folder/(label+'.fbx')),use_selection=True,object_types={'ARMATURE'},
            axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,
            bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')

    rig.animation_data.action = None
    for pb in rig.pose.bones: pb.rotation_quaternion = Quaternion(); pb.location = (0,0,0)
    scene.frame_set(1); bpy.context.view_layer.update()
    # Keep the legacy scavenger mesh/actions intact; it already has a segmented thorax.
    if kind != 'Scavenger':
        # Keep old export meshes hidden in the source, with distinct names. Blender
        # otherwise suffixes the new LOD names with .001 and breaks Unity LOD binding.
        for obj in list(bpy.data.objects):
            if obj.type == 'MESH' and obj.name in [kind+'_LOD0',kind+'_LOD1']:
                obj.name = kind+'_OriginalExport_'+obj.name[-4:]
        model = Model.__new__(Model); model.name = kind; model.parts = parts; model.rig = rig
        near = model.join_export(kind+'_LOD0',parts)
        far = model.join_export(kind+'_LOD1',parts,.3)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in [near,far,rig]: obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(project/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),
            use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,
            bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
        near.hide_render=True; near.hide_set(True); far.hide_render=True; far.hide_set(True)
    rig.animation_data.action = actions['Idle']; scene.frame_start=1; scene.frame_end=61; scene.frame_set(1)
    rig.show_in_front=True
    target = project / ('Art/Scavenger/Scavenger_Skeletal.blend' if kind=='Scavenger' else f'Art/Enemies/{kind}/{kind}_Skeletal.blend')
    bpy.ops.wm.save_as_mainfile(filepath=str(target))
    entry = {'bones':len(rig.data.bones),'blended_body_vertices':mixed,'actions':durations,'original_source':str(source.relative_to(project)),
             'skeletal_source':str(target.relative_to(project)), 'refinement':detail_stats}
    manifest[kind] = entry
    manifest_path.write_text(json.dumps(manifest,indent=2),encoding='utf8')
    print('ENEMY_SKELETON_READY '+kind+' '+json.dumps(entry),flush=True)
print('ENEMY_SKELETON_COMPLETE count='+str(len(manifest)),flush=True)
