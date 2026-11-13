"""Author weapon-specific upper-body clips without changing the supplied player skin."""
from pathlib import Path
import sys,json
source=Path(__file__).with_name('create_player_actions.py')
exec(compile(source.read_text(encoding='utf8').split('\nspecs=')[0],str(source),'exec'))

variants=[('AimPistol','AimPose',48),('ReloadPistol','Reload',78),
          ('CarryPistol','IdleCarry',48),('AimHeavy','AimPose',48),
          ('ReloadHeavy','Reload',78),('CarryHeavy','IdleCarry',48)]
manifest={};rig.animation_data_create()
for name,base,frames in variants:
    action=bpy.data.actions.new(name);action.use_fake_user=True;rig.animation_data.action=action
    scene.frame_start=1;scene.frame_end=frames+1
    for frame in range(frames+1):
        t=frame/frames;scene.frame_set(frame+1);pose(base,t)
        pistol='Pistol' in name;reload=name.startswith('Reload');carry=name.startswith('Carry')
        service=math.sin(math.pi*t)**2 if reload else 0
        rotate('Chest',up,(-6 if pistol else 4)*(1 if not reload else service))
        rotate('Shoulder_R',forward,(-3 if pistol else -7))
        rotate('Shoulder_L',forward,(2 if pistol else 7))
        chest=pos('Chest')
        rh=chest+vec(.17,-.13,.17) if carry else chest+vec(.18,-.025,.17)
        if not pistol:rh+=vec(-.006,-.012,.005)
        direction=(forward*.96-right*.10-up*.16).normalized() if carry and pistol else \
                  (forward*.88-right*.35-up*.16).normalized() if carry else forward
        lh=rh+direction*((.14 if pistol else .36)*unit)+up*(.015*unit)
        if carry and pistol:lh=chest+vec(-.23,-.21,.14)
        if reload:
            magazine=rh+vec(-.025,-.06 if pistol else -.13,.06 if pistol else .23)
            belt=pos('Hip')+vec(-.17,.02,.17)
            fetch=curve([(0,0),(.28,0),(.42,1),(.62,0),(1,0)],t)
            lh=magazine.lerp(belt,fetch)
            if t>.70:lh=magazine.lerp(rh+vec(.02,.08,.12),smooth((t-.70)/.08))
            if t>.90:lh=lh.lerp(rh+forward*((.14 if pistol else .36)*unit),smooth((t-.90)/.10))
            rotate('Neck',right,6*service);rotate('Head',up,-5*service)
        for side,suffix,target in [(-1,'L',lh),(1,'R',rh)]:
            solve('Arm_'+suffix,'Elbow_'+suffix,'Wrist_'+suffix,target,right*side*.36-forward*.26-up*.52)
        for bn in animated:bone(bn).keyframe_insert('rotation_quaternion',frame=frame+1,group=bn)
    bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'ARMATURE'},
        axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_bones=False,
        bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_step=1,
        bake_anim_simplify_factor=0,apply_unit_scale=True,path_mode='RELATIVE')
    manifest[name]={'frames':frames,'fps':30,'loop':not name.startswith('Reload')}
    print('WEAPON_ACTION_READY',name,flush=True)
art=root/'Art/FieldPrecision';art.mkdir(parents=True,exist_ok=True)
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(art/'TokaiTeio_WeaponActions.blend'))
(art/'WeaponActions.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
print('WEAPON_ACTIONS_COMPLETE variants=6 originalSkin=KEPT',flush=True)
