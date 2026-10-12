import bpy, json, sys
from pathlib import Path
root=Path(sys.argv[sys.argv.index('--')+1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root/'Assets/Resources/Player/TokaiTeio/source/1003_Tokai Teio.fbx'))
result=[]
for o in bpy.data.objects:
    item={'name':o.name,'type':o.type,'scale':list(o.scale),'dimensions':list(o.dimensions)}
    if o.type=='MESH':
        item.update(vertices=len(o.data.vertices),triangles=sum(len(p.vertices)-2 for p in o.data.polygons),materials=[m.name for m in o.data.materials],groups=len(o.vertex_groups))
    if o.type=='ARMATURE':
        item['bones']=[{'name':b.name,'head':list(b.head_local),'tail':list(b.tail_local)} for b in o.data.bones if b.name in ['Hips','Head','Chest','Arm_L','Elbow_L','Wrist_L','Foot_L'] or any(k in b.name for k in ['Thumb','Index','Middle','Ring','Pinky','Little','Finger'])]
    result.append(item)
(root/'Logs').mkdir(exist_ok=True)
(root/'Logs/PlayerModelInspection.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('PLAYER_INSPECTION_READY')
