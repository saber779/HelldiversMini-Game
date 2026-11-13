"""Build original ecology/industrial props and refine existing set dressing, with three LODs."""
import json, math, sys
from pathlib import Path
import bpy
sys.path.insert(0, str(Path(__file__).parent))
from game_art import Model, clear, material, studio_render

root = Path(sys.argv[sys.argv.index('--') + 1])
art = root / 'Art/Environment/Battlefield'
source = root / 'Assets/Art/Battlefield/Source'
surface = root / 'Assets/Resources/Environment/Battlefield/Surfaces'
manifest = {}
def box(m, n, c, s, region='armor'): return m.box(n, c, s, None, region)
def tube(m, n, p, r, region='steel', sides=10): return m.tube(n, p, r, None, region, sides)
def ball(m, n, c, r, region='ochre'): return m.ball(n, c, r, None, region, 12, 7)
def ring(m, n, c, radius, minor, region='steel'):
    p = [(c[0]+math.sin(i/24*math.tau)*radius, c[1], c[2]+math.cos(i/24*math.tau)*radius) for i in range(25)]
    tube(m,n,p,[minor]*25,region,6)
def atlas():
    return material(tuple(bpy.data.images.load(str(surface / (n+'.png'))) for n in
        ['Battlefield_BaseColor','Battlefield_Normal','Battlefield_MetallicSmoothness']))

for name in ['ReedCluster','DeadwoodRoot','FungalBloom','CableSpool','ServiceGantry','PumpStation',
             'SupplyCrate','CargoContainer','EggClutch']:
    clear()
    if name in ['SupplyCrate','CargoContainer','EggClutch']:
        bpy.ops.wm.open_mainfile(filepath=str(art/(name+'.blend')))
        original = list(bpy.data.collections['01 - Editable parts'].objects)
        for obj in list(bpy.data.objects):
            if obj.type == 'MESH' and obj not in original: bpy.data.objects.remove(obj,do_unlink=True)
        for collection in list(bpy.data.collections):
            if collection.name.startswith('01 - Editable parts.'):
                bpy.data.collections.remove(collection)
        m=Model(name, original[0].data.materials[0]); m.parts.extend(original)
    else: m=Model(name,atlas())
    if name=='ReedCluster':
        for i in range(18):
            a=i*2.399; radius=.25+(i%5)*.14; x=math.sin(a)*radius; z=math.cos(a)*radius; h=.65+(i%7)*.16
            tube(m,'Bent reed stem',[(x,-.03,z),(x+.06,h*.5,z+.03),(x+.18,h,z+.12)], [.014,.012,.004],'ochre',6)
            for side in [-1,1]:
                m.mesh('Curled lance leaf',[(x,h*.3,z),(x+side*.18,h*.52,z-.025),
                    (x+side*.42,h*.57,z+.05),(x+side*.22,h*.48,z+.065)],[(0,1,2),(0,2,3)],None,'green')
            if i%3==0: tube(m,'Reed seed head',[(x+.16,h-.18,z+.1),(x+.18,h+.07,z+.12)], [.032,.018],'ochre',8)
    elif name=='DeadwoodRoot':
        tube(m,'Gnarled weathered trunk',[(-.2,-.04,0),(0,.7,0),(.14,1.8,.08),(.33,2.7,.1)], [.46,.37,.23,.12],'ochre',12)
        for i in range(6):
            a=i/6*math.tau; x=math.sin(a); z=math.cos(a)
            tube(m,'Exposed root',[(0,.22,0),(x*.65,.09,z*.65),(x*1.4,-.015,z*1.4)], [.18,.09,.008],'ochre',8)
            tube(m,'Bark fissure',[(x*.32,.25,z*.32),(x*.29,1,z*.29),(x*.19+.14,1.7,z*.19)], [.019,.015,.007],'tissue',6)
        for side in [-1,1]: tube(m,'Broken upward bough',[(.07,1.35,0),(side*.7,1.8,.15),(side*1.1,2.35,.2)], [.16,.08,.02],'ochre',8)
    elif name=='FungalBloom':
        for i in range(9):
            a=i*2.399; r=.2+(i%4)*.32; h=.3+(i%5)*.22; x=math.sin(a)*r; z=math.cos(a)*r
            tube(m,'Fibrous fungal stalk',[(x,-.015,z),(x+.03,h*.7,z),(x+.1,h,z)], [.10,.075,.04],'tissue',8)
            ball(m,'Layered fungal cap',(x+.1,h,z),(.25+i%3*.08,.13,.3),'green')
            for k in range(5):
                angle=k/5*math.tau
                tube(m,'Cap radial gill',[(x+.1,h-.07,z),(x+.1+math.sin(angle)*.24,h-.04,z+math.cos(angle)*.24)], [.013,.005],'ochre',6)
    elif name=='CableSpool':
        tube(m,'Wound cable core',[(0,.14,0),(0,1.15,0)], [.61,.61],'rubber',24)
        for y in [.12,1.18]:
            tube(m,'Reinforced spool cheek',[(0,y-.07,0),(0,y+.07,0)],[.92,.92],'steel',24)
            ring(m,'Rolled outer flange',(0,y+.075,0),.85,.025)
        for i in range(15): ring(m,'Separated cable coil',(0,.22+i*.06,0),.625,.023,'rubber')
        tube(m,'Loose cable tail',[(.6,.1,0),(1.1,.035,.4),(1.7,.025,.3),(2,.02,-.1)],[.035]*4,'rubber',8)
        for a in range(8):
            angle=a/8*math.tau
            box(m,'Flange locking plate',(math.sin(angle)*.75,1.28,math.cos(angle)*.75),(.11,.04,.11),'ochre')
    elif name=='ServiceGantry':
        for side in [-1,1]:
            box(m,'Bolted ground footing',(side*2.1,.12,0),(.95,.24,.95),'ochre')
            box(m,'Portal structural column',(side*2.1,2.1,0),(.24,4.2,.3),'steel')
            for k in range(4):
                box(m,'Column reinforcement collar',(side*2.1,.4+k*.92,0),(.32,.09,.38),'armor')
            tube(m,'Triangulated top brace',[(side*2.1,3.2,0),(side*1.1,4.15,0)],[.07,.07])
        box(m,'Overhead I beam',(0,4.23,0),(4.65,.24,.3),'steel')
        box(m,'Travelling hoist trolley',(.5,4.02,0),(.75,.28,.6),'armor')
        tube(m,'Suspended hoist cable',[(.5,3.94,0),(.5,2.8,0)],[.022,.022],'rubber',8)
        tube(m,'Curved hoist hook',[(.5,2.8,0),(.5,2.59,0),(.65,2.5,0),(.8,2.6,0)],[.045]*4,'steel',8)
        for i in range(7): box(m,'Overhead hazard strip',(-1.5+i*.5,4.25,.17),(.2,.14,.03),'ochre')
    elif name=='PumpStation':
        box(m,'Skid platform',(0,.15,0),(3.5,.3,2.2),'ochre')
        tube(m,'Horizontal pump motor',[(-1.3,.8,0),(.3,.8,0)],[.44,.44],'armor',20)
        for i in range(9):
            tube(m,'Motor cooling ring',[(-1.2+i*.15,.8,0),(-1.16+i*.15,.8,0)],[.475,.475],'steel',16)
        ball(m,'Cast pump casing',(.55,.8,0),(.6,.55,.53),'steel')
        tube(m,'Raised discharge pipe',[(.75,1.2,0),(.75,2.3,0),(1.15,2.55,0),(1.65,2.55,0)],[.16]*4,'steel',12)
        for y in [1.55,2.14]: ring(m,'Pipe coupling flange',(.75,y,0),.24,.035)
        box(m,'Control enclosure',(-1.15,1.6,.5),(.62,.75,.36),'armor')
        box(m,'Recessed control screen',(-1.15,1.67,.69),(.39,.32,.02),'rubber')
        for i in range(3): ball(m,'Status indicator',(-1.32+i*.17,1.41,.70),(.035,.035,.015),'optic')
        tube(m,'Curved intake',[(-.1,.75,0),(-.1,.55,-.9),(-.1,.2,-1.5)],[.17]*3,'steel',12)
    elif name=='SupplyCrate':
        for side in [-1,1]:
            box(m,'Hinge knuckle',(side*.43,1,.49),(.23,.09,.09),'steel')
            box(m,'Inset side grip',(side*.71,.66,0),(.02,.17,.35),'rubber')
        box(m,'Stamped inventory plaque',(0,.4,-.486),(.45,.2,.025),'ochre')
        for i in range(4): box(m,'Inventory embossed bar',(-.14+i*.09,.4,-.506),(.025,.12,.012),'rubber')
    elif name=='CargoContainer':
        for z in [-.7,.7]:
            for y in [.25,1.3,2.35]: box(m,'Door locking bracket',(2.99,y,z),(.11,.10,.19),'rubber')
            box(m,'Door lever',(3.02,1.14,z),(.05,.07,.36),'ochre')
        for x in [-2.6,2.6]:
            for z in [-1.1,1.1]: box(m,'Lower corner casting',(x,.1,z),(.23,.18,.23),'steel')
        box(m,'Stamped cargo ID plaque',(0,1.9,1.31),(1.3,.39,.035),'rubber')
        for i in range(6): box(m,'Cargo identification bar',(-.45+i*.18,1.9,1.34),(.06,.25,.025),'ochre')
    else:
        for i in range(10):
            a=i/10*math.tau
            tube(m,'Rooted incubation tendril',[(0,.06,0),(math.sin(a)*1.1,.07,math.cos(a)),
                (math.sin(a)*1.65,.015,math.cos(a)*1.3)],[.05,.032,.005],'tissue',6)
    lods=[m.join_export(name+'_LOD'+str(i),m.parts,ratio) for i,ratio in enumerate([1,.38,.12])]
    bpy.ops.object.select_all(action='DESELECT')
    for obj in lods: obj.select_set(True)
    source.mkdir(parents=True,exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(source/(name+'.fbx')),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
    for obj in lods: obj.hide_render=True;obj.hide_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(art/(name+'.blend')))
    manifest[name]={'lodTriangles':[len(o.data.polygons) for o in lods],'editableParts':len(m.parts)}
    studio_render(art/'Previews/FieldProps'/(name+'.png'),(0,1,0),4 if name!='ServiceGantry' else 6)
    print('FIELD_PROP '+name+' '+json.dumps(manifest[name]),flush=True)
(art/'FieldProps.asset.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('FIELD_PROPS_COMPLETE models=9 new=6 refined=3',flush=True)
