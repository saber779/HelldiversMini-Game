"""Editable keyframed actions on the supplied Tokai Teio skeleton; no mesh changes."""
import bpy, math, sys, json
from pathlib import Path
from mathutils import Vector, Quaternion, Matrix

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
out=root/'Assets/Animations/Player/TokaiTeio/Source'; out.mkdir(parents=True,exist_ok=True)
art=root/'Art/Player'; art.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root/'Assets/Resources/Player/TokaiTeio/refined/TokaiTeio_Refined.fbx'))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
scene=bpy.context.scene; scene.render.fps=30
rest={b.name:b.matrix.copy() for b in rig.pose.bones}
points={n:rig.matrix_world@m.translation for n,m in rest.items()}
aliases={name:('Ankle_'+name[-1] if name.startswith('Foot_') and name not in rest else name) for name in ['Foot_L','Foot_R']}
for alias,name in aliases.items(): points[alias]=points[name]
def bone(name): return rig.pose.bones[aliases.get(name,name)]
up=(points['Head']-points['Hip']).normalized()
right=(points['Wrist_R']-points['Wrist_L']).normalized()
# The FBX/Unity basis conversion reflects handedness. In the source scene the
# model faces up cross right; using the opposite pole bent Unity knees backwards.
forward=up.cross(right).normalized(); up=right.cross(forward).normalized()
world_vertices=[o.matrix_world@v.co for o in meshes for v in o.data.vertices]
height=max(p.dot(up) for p in world_vertices)-min(p.dot(up) for p in world_vertices)
unit=height/1.78
def vec(x=0,y=0,z=0): return (right*x+up*y+forward*z)*unit
def pos(name): return rig.matrix_world@bone(name).matrix.translation
def world_matrix(name): return rig.matrix_world@bone(name).matrix
def set_world(name,matrix):
    bone(name).matrix=rig.matrix_world.inverted()@matrix
    bpy.context.view_layer.update()
def rotate(name,axis,degrees):
    m=world_matrix(name); pivot=m.translation.copy()
    q=Quaternion(axis,math.radians(degrees)); m=q.to_matrix().to_4x4()@m
    m.translation=pivot; set_world(name,m)
def local_rotate(name,axis,degrees):
    b=bone(name)
    b.rotation_quaternion=b.rotation_quaternion@Quaternion(axis,math.radians(degrees))
def limb_frame(direction,normal):
    y=direction.normalized()
    x=(normal-y*normal.dot(y)).normalized()
    z=x.cross(y).normalized()
    return Matrix((x,y,z)).transposed().to_4x4()
def solve(upper,lower,end,target,pole):
    a,b,c=pos(upper),pos(lower),pos(end)
    l1,l2=(b-a).length,(c-b).length
    direction=(target-a).normalized()
    # Keep the throw elbow slightly flexed. Driving exactly to full extension
    # creates a knee/elbow angle singularity and sharp source-keyframe changes.
    reach=(l1+l2)*(.96 if upper.startswith('Arm_') else .985)
    d=max(abs(l1-l2)+.00001,min((target-a).length,reach))
    bend=pole-direction*pole.dot(direction)
    if bend.length<.00001: bend=forward.copy()
    bend.normalize(); along=(l1*l1+d*d-l2*l2)/(2*d)
    knee=a+direction*along+bend*math.sqrt(max(0,l1*l1-along*along))
    # Define the bend plane explicitly. Shortest-arc rotations from a T-pose
    # changed upper-arm twist abruptly as the throw crossed the shoulder.
    source_normal=(c-a).cross(pole).normalized()
    normal=direction.cross(bend).normalized()
    upper_matrix,lower_matrix=world_matrix(upper),world_matrix(lower)
    m=limb_frame(knee-a,normal)@limb_frame(b-a,source_normal).inverted()@upper_matrix
    m.translation=a; set_world(upper,m)
    m=limb_frame(a+direction*d-knee,normal)@limb_frame(c-b,source_normal).inverted()@lower_matrix
    m.translation=knee; set_world(lower,m)

core=['Hip','Waist','Spine','Chest','Neck','Head','Shoulder_L','Shoulder_R','Arm_L','Arm_R',
      'Elbow_L','Elbow_R','Wrist_L','Wrist_R','Thigh_L','Thigh_R','Knee_L','Knee_R','Foot_L','Foot_R']
finger_names=[b.name for b in rig.pose.bones if any(b.name.startswith(d+'_0') for d in ['Thumb','Index','Middle','Ring','Pinky'])
              and b.name.endswith(('_L','_R'))]
animated=core+finger_names
for b in rig.pose.bones: b.rotation_mode='QUATERNION'

def smooth(t): t=max(0,min(1,t)); return t*t*(3-2*t)
def curve(keys,t):
    for i in range(1,len(keys)):
        if t<=keys[i][0]:
            a,b=keys[i-1],keys[i]; f=smooth((t-a[0])/(b[0]-a[0]))
            return a[1]*(1-f)+b[1]*f
    return keys[-1][1]

def pose(name,t):
    for b in rig.pose.bones: b.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.update()
    phase=t*math.tau; walk=name.startswith('Walk'); run=name.startswith('Run'); moving=walk or run
    crouch=name.startswith('Crouch'); prone=name.startswith('Prone')
    stance_moving=name.startswith('CrouchWalk') or name.startswith('ProneCrawl')
    motion=right*(-1 if name.endswith('Left') else 1) if name.endswith(('Left','Right')) else forward*(-1 if name.endswith('Backward') else 1)
    lateral=name.endswith(('Left','Right')); backward=name.endswith('Backward')
    air=name in ['JumpRise','JumpFall','JumpLand','DiveFlight','DiveRecover']
    # Torso counter rotation and restrained breathing. Pose curves do not translate the root.
    rotate('Hip',up,math.sin(phase)*(-4.5 if run else -3 if walk else .3))
    rotate('Waist',forward,math.sin(phase)*(2.2 if run else 1.1 if walk else .2))
    rotate('Spine',right,5 if run else 2.5 if walk else math.sin(phase)*.7)
    rotate('Chest',up,math.sin(phase)*(3 if run else 1.8 if walk else .4))
    rotate('Neck',right,-2 if moving else -.7)
    rotate('Head',up,math.sin(phase)*.6)
    if lateral:
        rotate('Spine',forward,(-1 if name.endswith('Left') else 1)*(4 if run else 2))
    if name in ['MoveStart','MoveStop']:
        lean=curve([(0,0),(.18,4.5),(.42,5.5),(.74,1.5),(1,0)],t) if name=='MoveStart' else \
            -curve([(0,0),(.16,5),(.38,4),(.68,1),(1,0)],t)
        rotate('Hip',right,lean*.25); rotate('Spine',right,lean*.75); rotate('Neck',right,-lean*.4)
        rotate('Chest',up,curve([(0,0),(.24,-2.5),(.56,1),(1,0)],t))
    if name in ['TurnLeft','TurnRight']:
        turn=(-1 if name=='TurnLeft' else 1)*curve([(0,0),(.18,5),(.42,8),(.75,2),(1,0)],t)
        rotate('Hip',up,turn); rotate('Chest',up,-turn*.55); rotate('Head',up,-turn*.3)
        rotate('Waist',forward,-turn*.15)
    if air:
        lean=curve([(0,1),(.30,4),(.70,2),(1,0)],t) if name=='JumpLand' else 2
        rotate('Spine',right,lean); rotate('Neck',right,-lean)
        if name=='DiveFlight':
            rotate('Neck',right,-18); rotate('Head',right,-16)
        if name=='DiveRecover':
            rotate('Chest',right,curve([(0,4),(.35,-8),(.72,-4),(1,0)],t))
            rotate('Neck',right,curve([(0,-18),(.60,-6),(1,0)],t))
    if name=='Reload':
        rotate('Chest',up,curve([(0,0),(.20,-4),(.38,-2),(.56,3),(.70,-2),(.90,0),(1,0)],t))
        rotate('Chest',right,curve([(0,0),(.22,2.5),(.54,3),(.74,1.5),(1,0)],t))
        rotate('Head',right,curve([(0,0),(.18,5),(.44,7),(.68,3),(.90,0),(1,0)],t))
    if name=='ThrowReady':
        rotate('Chest',up,-8)
        rotate('Spine',right,-2)
    if name=='Throw':
        # Windup belongs to the held right-button pose; release immediately
        # continues into the forward stroke and recovery used by gameplay.
        rotate('Chest',up,curve([(0,-8),(.30,12),(.62,6),(1,0)],t))
        rotate('Spine',right,curve([(0,-2),(.30,7),(.62,2),(1,0)],t))
    if crouch:
        rotate('Spine',right,14); rotate('Chest',right,-4); rotate('Neck',right,-10)
        rotate('Hip',up,math.sin(phase)*2 if stance_moving else 0)
    if prone:
        # The imported Unity basis reflects the source right-axis rotation.
        # Positive source angles lift the face away from the ground after the
        # runtime body rotates forward; negative angles folded it into the dirt.
        rotate('Spine',right,6); rotate('Chest',right,4)
        rotate('Neck',right,25); rotate('Head',right,18)
        rotate('Hip',up,math.sin(phase)*2.5 if stance_moving else 0)
    # Contact / toe-off / swing / heel contact, left and right offset half a cycle.
    for side,suffix in [(-1,'L'),(1,'R')]:
        p=(t+(0 if side<0 else .5))%1
        foot=points['Foot_'+suffix].copy()
        if crouch:
            # The runtime pivot drops 32 cm; author matching foot reach and a
            # forward anatomical knee pole instead of scaling the whole avatar.
            travel=0; lift=0
            if stance_moving:
                stance=.65
                if p<stance: travel=.14*(1-2*p/stance)
                else:
                    swing=(p-stance)/(1-stance)
                    travel=.14*(-1+2*smooth(swing)); lift=math.sin(math.pi*swing)*.075
            foot+=vec(0,.32+lift,.035)+motion*(travel*unit)
        elif prone:
            # After the 88-degree body pivot these folded legs lie behind the
            # chest. Opposite knee advances produce a low belly crawl.
            crawl_phase=phase+(0 if side<0 else math.pi)
            knee_advance=(.11*math.sin(crawl_phase)*(-1 if backward else 1)) if stance_moving else 0
            side_step=motion.dot(right)*.055*math.sin(crawl_phase) if stance_moving else 0
            foot+=vec(side*.07+side_step,.12+knee_advance,.255+(.025*math.sin(crawl_phase) if stance_moving else 0))
        elif moving:
            # Match PlayerFootPlacement's contact timing; the IK pass should
            # refine an authored step rather than fight a different gait.
            stance=.46 if walk else .32
            if lateral: stance=.42 if walk else .24
            stride=(.22 if walk else .34)*(.62 if lateral else .75 if backward else 1)
            if p<stance:
                z=stride*(1-2*p/stance); lift=0
            else:
                swing=(p-stance)/(1-stance); z=stride*(-1+2*smooth(swing))
                lift=math.sin(math.pi*swing)*((.10 if walk else .21) if lateral else (.14 if walk else .32))
            # Slightly flexed contact avoids straight-knee locking.
            foot+=vec(0,(.025 if walk else .045)+lift,0)+motion*(z*unit)
        elif air:
            if name=='JumpRise':
                lift=curve([(0,.025),(.38,.16),(.75,.22),(1,.18)],t)
                reach=(.12 if side<0 else -.08)*smooth(t/.4)
            elif name=='JumpFall':
                lift=curve([(0,.18),(.55,.12),(1,.045)],t); reach=(.12 if side<0 else -.08)*(1-smooth(t))
            elif name=='JumpLand':
                lift=curve([(0,.045),(.22,.14),(.55,.07),(1,.014)],t); reach=0
            elif name=='DiveFlight':
                lift=curve([(0,.06),(.45,.11),(1,.07)],t)+side*.015*math.sin(math.pi*t)
                reach=-.055
            else:
                lift=curve([(0,.07),(.36,.27 if side<0 else .21),(.74,.11),(1,.014)],t)
                reach=curve([(0,-.055),(.42,.22 if side<0 else .11),(.80,.08),(1,0)],t)
            foot+=vec(0,lift,reach)
        elif name in ['MoveStart','MoveStop']:
            foot+=vec(0,.014+math.sin(math.pi*t)*(.055 if side<0 else .02),
                      math.sin(math.pi*t)*(.08 if side<0 else -.055)*(1 if name=='MoveStart' else -1))
        elif name in ['TurnLeft','TurnRight']:
            foot+=vec(0,.014+math.sin(math.pi*t)*(.04 if side<0 else .025),0)
        else: foot+=vec(0,.014,0)
        solve('Thigh_'+suffix,'Knee_'+suffix,'Foot_'+suffix,foot,forward)
        if air or crouch or moving:
            # A child ankle inherits the solved shin rotation. Leaving that
            # unchanged curls the whole boot upwards as the knee flexes.
            # Author the boot orientation independently, keeping toes forward.
            m=rig.matrix_world@rest[aliases['Foot_'+suffix]]; m.translation=pos('Foot_'+suffix)
            set_world('Foot_'+suffix,m)
            pitch=0 if crouch else curve([(0,2),(.45,10),(1,4)],t) if name=='JumpRise' else \
                curve([(0,4),(.6,0),(1,-4)],t) if name=='JumpFall' else \
                curve([(0,-4),(.24,3),(1,0)],t) if name=='JumpLand' else \
                10 if name=='DiveFlight' else curve([(0,10),(.45,5),(1,0)],t)
            if moving:
                # Heel contact, flat support, toe-off, then a relaxed swing.
                # Orient boots independently of the shin rather than inheriting its twist.
                pitch=curve([(0,-5),(.22,0),(.72,0),(1,10)],p/stance) if p<stance else \
                    curve([(0,10),(.35,-8),(1,-5)],(p-stance)/(1-stance))
                if lateral: pitch*=.45
            rotate('Foot_'+suffix,right,-pitch)
        else:
            rotate('Foot_'+suffix,right,(-12*math.sin(p*math.pi*2) if moving and not lateral else 0))
    chest=pos('Chest'); raised=name in ['AimPose','Reload']
    right_hand=chest+vec(.18,-.015,.14) if raised else chest+vec(.15,-.12,.10)
    carry=(forward*.78-right*.56-up*.18).normalized()
    gun_dir=forward if raised else carry
    left_hand=right_hand+gun_dir*(.42*unit)+up*(.04*unit)
    if crouch:
        right_hand=chest+vec(.18,-.06,.18)
        left_hand=right_hand+forward*(.36*unit)+up*(.03*unit)
    if prone:
        # Runtime weapon IK follows the world-facing aim; these author the
        # shoulders, elbows and neck to brace against a horizontal body.
        right_hand=chest+vec(.18,.28,.02)
        left_hand=chest+vec(-.14,.48,.05)
        if stance_moving:
            left_hand+=vec(.02*math.sin(phase),-.08*math.sin(phase),0)
    if moving:
        # Both hands stay on the rifle while the bent arms carry it through
        # a visible arc. Free-hand windmilling is reserved for a held throwable.
        carry_swing=vec(math.sin(phase)*(.012 if walk else .022),
                        math.sin(phase*2)*(.014 if walk else .030),
                        math.cos(phase)*(.018 if walk else .040))
        right_hand+=carry_swing; left_hand+=carry_swing
    overhead=1 if name=='DiveFlight' else 1-smooth(t) if name=='DiveRecover' else 0
    if overhead:
        raised_hand=chest+vec(.21,.35,-.04)
        raised_dir=(-right*.96+up*.24-forward*.10).normalized()
        right_hand=right_hand.lerp(raised_hand,overhead)
        left_hand=left_hand.lerp(raised_hand+raised_dir*(.30*unit),overhead)
    if name in ['ThrowableHold','ThrowReady','Throw']:
        windup=1 if name=='ThrowReady' else 0
        follow=0
        if name=='Throw':
            windup=curve([(0,1),(.30,0),(1,0)],t)
            follow=curve([(0,0),(.36,1),(.62,.5),(1,0)],t)
        right_hand=chest+vec(.26+.06*windup-.08*follow,-.18+.32*windup+.11*follow,.13-.19*windup+.32*follow)
        left_hand=chest+vec(-.25,-.18,.17)
    if name=='Reload':
        belt=pos('Hip')+vec(-.17,.02,.17)
        magazine=right_hand+vec(-.03,-.15,.23)
        bolt=right_hand+vec(.04,.13,.16)
        fetch=curve([(0,0),(.28,0),(.42,1),(.64,0),(1,0)],t)
        left_hand=magazine.lerp(belt,fetch)
        if t>.74: left_hand=magazine.lerp(bolt,smooth((t-.74)/.06))
        if t>.90: left_hand=left_hand.lerp(right_hand+forward*(.42*unit)+up*(.04*unit),smooth((t-.90)/.10))
    for side,suffix,target in [(-1,'L',left_hand),(1,'R',right_hand)]:
        rotate('Shoulder_'+suffix,forward,side*-6)
        elbow_swing=math.sin(phase+(0 if side<0 else math.pi))*(.10 if run else .045 if walk else 0)
        pole=(right*side*.32-forward*(.30+elbow_swing)-up*.55).lerp(
            right*side*.48-forward*.30+up*.04,overhead)
        if prone: pole=right*side*.45+forward*.25-up*.16
        solve('Arm_'+suffix,'Elbow_'+suffix,'Wrist_'+suffix,target,pole)
    for name_f in finger_names:
        segment=int(name_f.split('_')[1]); angle=18 if name_f.startswith('Thumb') else [0,32,52,24][segment]
        if name_f.startswith('Index') and name_f.endswith('_R'): angle*=.5
        if name_f.endswith('_L') and name in ['ThrowableHold','ThrowReady','Throw']: angle*=.35
        local_rotate(name_f,Vector((1,0,0)),angle)
    bpy.context.view_layer.update()

specs=[('IdleCarry',48,True),('WalkCarry',25,True),('RunCarry',18,True),('AimPose',48,True),
       ('Reload',78,False),('ThrowableHold',48,True),('ThrowReady',36,True),('Throw',23,False)]
specs += [(name,25 if name.startswith('Walk') else 18,True) for name in
          ['WalkLeft','WalkRight','WalkBackward','RunLeft','RunRight','RunBackward']]
specs += [('MoveStart',18,False),('MoveStop',18,False),('TurnLeft',18,False),('TurnRight',18,False),
          ('JumpRise',18,False),('JumpFall',20,False),('JumpLand',16,False),('DiveFlight',24,False),('DiveRecover',27,False)]
stance_specs=[('CrouchIdle',48,True),('CrouchWalkCarry',36,True),('CrouchWalkLeft',36,True),
              ('CrouchWalkRight',36,True),('CrouchWalkBackward',36,True),('ProneIdle',48,True),
              ('ProneCrawlCarry',48,True),('ProneCrawlLeft',48,True),('ProneCrawlRight',48,True),
              ('ProneCrawlBackward',48,True),('ProneAim',48,True)]
specs+=stance_specs
stances_only='--stances-only' in sys.argv
if stances_only: specs=stance_specs
manifest={}
rig.animation_data_create()
for name,frames,loop in specs:
    action=bpy.data.actions.new(name); action.use_fake_user=True; rig.animation_data.action=action
    scene.frame_start=1; scene.frame_end=frames+1
    for frame in range(frames+1):
        scene.frame_set(frame+1); pose(name,frame/frames)
        for bone_name in animated:
            b=bone(bone_name)
            b.keyframe_insert('rotation_quaternion',frame=frame+1,group=bone_name)
    # Separate animation-only FBXs retain the original skeleton hierarchy and metre scale.
    bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active=rig
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'ARMATURE'},
        axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_bones=False,
        bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_step=1,
        bake_anim_simplify_factor=0,apply_unit_scale=True,path_mode='RELATIVE')
    manifest[name]={'frames':frames,'fps':30,'seconds':frames/30,'loop':loop,'animated_bones':len(animated)}
    print('PLAYER_ACTION_READY '+name,flush=True)

# Save a separate editable animation scene with the same mesh, materials and rig.
rig.animation_data.action=bpy.data.actions['ProneCrawlCarry' if stances_only else 'RunCarry']; scene.frame_start=1; scene.frame_end=49 if stances_only else 19; scene.frame_set(1)
for image in bpy.data.images:
    candidates=[root/'Assets/Resources/Player/TokaiTeio/textures'/Path(image.filepath).name,
                root/'Assets/Resources/Player/TokaiTeio/refined'/Path(image.filepath).name]
    for candidate in candidates:
        if candidate.exists(): image.filepath=str(candidate); image.reload(); break
helper=bpy.data.objects.new('Display scale to metres',None); scene.collection.objects.link(helper)
for o in list(scene.objects):
    if o!=helper and o.parent is None: o.parent=helper
helper.scale=(1/unit,)*3
scene.unit_settings.system='METRIC'
scene.timeline_markers.new('Left contact',frame=1); scene.timeline_markers.new('Right contact',frame=10)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.shading.type='MATERIAL'; area.spaces.active.region_3d.view_distance=2.7
            area.spaces.active.region_3d.view_location=(0,0,.9)
        if area.type=='DOPESHEET_EDITOR': area.spaces.active.mode='ACTION'
bpy.context.view_layer.objects.active=rig; bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(art/('TokaiTeio_Stances.blend' if stances_only else 'TokaiTeio_Actions.blend')))
(art/('PlayerStances.asset.json' if stances_only else 'PlayerActions.asset.json')).write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('PLAYER_ACTIONS_COMPLETE count='+str(len(specs)),flush=True)
