import bpy,sys,json
from pathlib import Path
root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
for kind in ['Warrior','Hunter','Charger','Trooper','Hulk']:
    path=root/f'Art/Enemies/{kind}/{kind}_Skeletal.blend'
    bpy.ops.wm.open_mainfile(filepath=str(path))
    coll=next(c for c in bpy.data.collections if c.name.startswith('01'))
    parts=[o for o in coll.objects if o.type=='MESH']
    print('PART_INSPECT '+kind+' '+json.dumps([(o.name,len(o.data.vertices),[g.name for g in o.vertex_groups][:3]) for o in parts]),flush=True)
