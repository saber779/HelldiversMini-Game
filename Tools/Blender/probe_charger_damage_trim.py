import bpy,json,sys
from pathlib import Path
root=Path(sys.argv[sys.argv.index('--')+1])
bpy.ops.wm.open_mainfile(filepath=str(root/'Art/Enemies/Charger/Charger_Skeletal.blend'))
c=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'));result={}
for obj in c.objects:
    if obj.type!='MESH' or not any(term in obj.name.lower() for term in ['rim','ridge','seam','lip','plate']):continue
    bounds={name:[round(fn(v.co[i] for v in obj.data.vertices),5) for i in [0,2,1]] for name,fn in [('low',min),('high',max)]}
    uv=obj.data.uv_layers.active.data
    bounds.update(bones=[g.name for g in obj.vertex_groups],uv_y_low=round(min(x.uv.y for x in uv),5),
      uv_y_high=round(max(x.uv.y for x in uv),5),uv_y_mean=round(sum(x.uv.y for x in uv)/len(uv),5))
    result[obj.name]=bounds
(root/'Art/ChargerDamageTrimProbe.json').write_text(json.dumps(result,indent=2))
print(json.dumps(result,indent=2),flush=True)
