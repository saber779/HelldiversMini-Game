"""Source-level anatomy audit: flags genuinely missing central neck geometry.
Measuring only the rest bounds cannot prove connection, so report collar parts too.
"""
import bpy,json,sys
from pathlib import Path
root=Path(sys.argv[sys.argv.index('--')+1]);results={}
names=['Scavenger','Warrior','Charger','Hunter','BileSpewer','Titan','HiveGuard','BroodCommander','Stalker','Shrieker','PheromoneCaller',
  'Trooper','Berserker','Devastator','ScoutStrider','Hulk','RocketTrooper','RocketDevastator','AnnihilatorTank','Gunship']
for kind in names:
    path=root/('Art/Scavenger/Scavenger_Skeletal.blend' if kind=='Scavenger' else f'Art/Enemies/{kind}/{kind}_Skeletal.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path));rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    parts=[o for o in collection.objects if o.type=='MESH'];organic='Thorax' in rig.data.bones
    axis=1 if organic else 2
    head=[o for o in parts if 'Head Joint' in [g.name for g in o.vertex_groups] and
      any(w in o.name.lower() for w in ['cranial armour','skull','head shell','head carapace'])]
    body=[o for o in parts if any(w in o.name.lower() for w in ['soft jointed abdomen','load bearing torso','thorax shell','thorax plate'])]
    collars=[o.name for o in parts if any(w in o.name.lower() for w in ['neck','throat','cervical'])]
    gap=None
    if head and body:
        front=max(v.co[axis] for o in body for v in o.data.vertices)
        back=min(v.co[axis] for o in head for v in o.data.vertices)
        gap=round(max(0,back-front),4)
    results[kind]={'organic':organic,'body_to_head_gap_without_connectors_m':gap,'connectors':collars,
      'missing_connector_warning':bool(gap is not None and gap>.08 and not collars),'editable_parts':len(parts),'bones':len(rig.data.bones)}
    print('ANATOMY_CONTINUITY_PROBE '+kind+' '+json.dumps(results[kind]),flush=True)
(root/'Art/EnemyAnatomyContinuityProbe.json').write_text(json.dumps(results,indent=2),encoding='utf8')
