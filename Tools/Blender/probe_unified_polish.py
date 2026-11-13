import bpy, sys, json
from pathlib import Path
root = Path(sys.argv[sys.argv.index('--') + 1])
report = {}
paths = [root/'Art/Weapons/PrimaryLiberator.blend', root/'Art/Weapons/TacticalMachineGun.blend',
         root/'Art/Enemies/Hunter/Hunter_Skeletal.blend', root/'Art/Enemies/Devastator/Devastator_Skeletal.blend',
         root/'Art/Environment/Boulder0.blend', root/'Art/Player/TokaiTeio_Refined.blend']
for path in paths:
    bpy.ops.wm.open_mainfile(filepath=str(path))
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    report[path.stem] = {'meshes': [{'name': o.name, 'vertices': len(o.data.vertices),
        'location': list(o.location), 'dimensions': list(o.dimensions),
        'materials': [m.name for m in o.data.materials if m], 'groups': [g.name for g in o.vertex_groups][:5],
        'modifiers': [m.type for m in o.modifiers]} for o in meshes][:55],
        'bones': {o.name: [b.name for b in o.data.bones] for o in bpy.data.objects if o.type == 'ARMATURE'},
        'empties': {o.name: list(o.location) for o in bpy.data.objects if o.type == 'EMPTY'}}
out = root/'Art/UnifiedPolish'
out.mkdir(exist_ok=True)
(out/'SourceProbe.json').write_text(json.dumps(report, indent=2), encoding='utf8')
print('UNIFIED_PROBE_PASS', flush=True)
