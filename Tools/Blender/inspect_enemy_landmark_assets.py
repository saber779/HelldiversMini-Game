import bpy, json, sys
from pathlib import Path
root=Path(sys.argv[sys.argv.index('--')+1])
from mathutils import Vector
def tuple_vertex(o,high):
    f=max if high else min
    return Vector(tuple(f(v.co[i] for v in o.data.vertices) for i in range(3)))
result={}
for kind in ['BileSpewer','PheromoneCaller','Charger','BroodCommander','Hulk','Devastator','Titan']:
    bpy.ops.wm.open_mainfile(filepath=str(root/f'Art/Enemies/{kind}/{kind}_Skeletal.blend'))
    rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    parts=[o for o in collection.objects if o.type=='MESH']
    def xyz(v): return [round(v.x,4),round(v.z,4),round(v.y,4)]
    data={'bones':{b.name:{'head':xyz(b.head_local),'parent':b.parent.name if b.parent else None} for b in rig.data.bones},
          'parts':{o.name:{'groups':[g.name for g in o.vertex_groups],
                    'low':xyz(tuple_vertex(o,False)),'high':xyz(tuple_vertex(o,True))} for o in parts}}
    result[kind]=data
    print('INSPECT '+kind+' '+json.dumps(data),flush=True)
target=root/'Art/EnemyLandmarkAssetProbe.json'
target.write_text(json.dumps(result,indent=2),encoding='utf8')
