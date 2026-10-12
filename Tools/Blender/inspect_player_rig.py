import bpy, sys, json
from pathlib import Path
root=Path(sys.argv[sys.argv.index('--')+1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root/'Assets/Resources/Player/TokaiTeio/refined/TokaiTeio_Refined.fbx'))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
names=['Hips','Hip','Pelvis','Spine','Chest','Neck','Head','Shoulder_L','Arm_L','Elbow_L','Wrist_L','Hand_Attach_R','Arm_R','Elbow_R','Wrist_R','Thigh_L','Knee_L','Foot_L','Thigh_R','Knee_R','Foot_R']
result={'rig':rig.name,'matrix':list(map(list,rig.matrix_world)),'bones':{}}
for name in names:
    b=rig.pose.bones.get(name)
    if b: result['bones'][name]={'parent':b.parent.name if b.parent else None,'head':list(rig.matrix_world@b.head),
                              'matrix':list(map(list,(rig.matrix_world@b.matrix).to_3x3()))}
(root/'Logs/PlayerRigAxes.json').write_text(json.dumps(result,indent=2))
print(json.dumps(result))
